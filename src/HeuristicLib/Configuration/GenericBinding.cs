namespace HEAL.HeuristicLib.Configuration;

/// <summary>Matches CLR signatures structurally for description binding, catalog matches and document reading.</summary>
/// <remarks>
/// A match lists the configuration's arguments in declaration order. An unbound argument remains the configuration's own
/// generic parameter. Any other generic parameter, such as one that a partially bound slot leaves open, stands for an unknown
/// type: it fits anything and binds nothing, while the known parts around it still have to agree. A slot typed by a generic
/// parameter accepts what all of its type constraints accept. Inference unifies type arguments exactly. A closed configuration
/// in a closed slot has nothing to infer and fits by CLR assignability, which includes declared variance.
/// </remarks>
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
        var matches = Matches(configuration, slot);
        if (matches.Count == 0)
            throw new InvalidOperationException($"{configuration} is incompatible with slot {slot}.");
        foreach (var (pattern, actual) in inputs)
        {
            matches = Refine(configuration, matches, pattern, actual);
            if (matches.Count == 0)
                throw new InvalidOperationException($"{actual} conflicts with {pattern} for {configuration} in {slot}.");
        }
        var (arguments, ambiguous) = Summarize(configuration, matches);
        return ambiguous
            ? throw new InvalidOperationException($"Ambiguous binding for {configuration} in {slot}. Multiple contracts match.")
            : arguments;
    }

    /// <summary>One match per contract of the configuration that fits the slot, starting from the arguments already known.</summary>
    /// <remarks>Several matches can agree on every argument. They still differ in how they would bind the slot's open parts.</remarks>
    internal static List<Type[]> Matches(Type configuration, Type slot, IReadOnlyList<Type>? known = null)
    {
        var parameters = configuration.GetGenericArguments();
        List<Type[]> matches = [known?.ToArray() ?? parameters];
        if (!configuration.ContainsGenericParameters && !slot.ContainsGenericParameters)
            return slot.IsAssignableFrom(configuration) ? matches : [];
        foreach (var target in Targets(slot))
            matches = [.. matches.SelectMany(match => Contracts(configuration)
                .Select(contract => Match(parameters, contract, target, match))).OfType<Type[]>()];
        return matches;
    }

    /// <summary>Narrows the matches by a child of a known type in a slot declared with the configuration's arguments.</summary>
    /// <remarks>A child bound to an argument supplies its own type. A declared contract binds through any matching contract of the child.</remarks>
    internal static List<Type[]> Refine(Type configuration, List<Type[]> matches, Type pattern, Type actual)
    {
        var parameters = configuration.GetGenericArguments();
        IEnumerable<Type> contracts = pattern.IsGenericParameter ? [actual] : Contracts(actual);
        return Distinct(matches.SelectMany(match => contracts
            .Select(contract => Match(parameters, pattern, contract, match))).OfType<Type[]>());
    }

    /// <summary>The arguments that every match agrees on. Ambiguous when the matches disagree on any argument.</summary>
    internal static (Type[] Arguments, bool Ambiguous) Summarize(Type configuration, List<Type[]> matches)
    {
        var distinct = Distinct(matches);
        if (distinct.Count == 1)
            return (distinct[0], false);
        var parameters = configuration.GetGenericArguments();
        var arguments = parameters.Select((parameter, i) => distinct.All(match => match[i] == distinct[0][i]) ? distinct[0][i] : parameter);
        return ([.. arguments], true);
    }

    /// <summary>Whether a configuration type, possibly open, can fill the slot.</summary>
    internal static bool Fits(Type type, Type slot) => Matches(type, slot).Count > 0;

    /// <summary>The ways an option's arguments satisfy every type constraint of a choice parameter.</summary>
    /// <remarks>
    /// The constraints read the owner's other arguments, so a known argument binds the option and an unknown one fits anything.
    /// The parameter itself stays unknown: a slot that binds it is compared with the closed option afterwards. Special
    /// constraints, such as <c>class</c>, are checked when the owner is closed.
    /// </remarks>
    internal static List<Type[]> OptionMatches(Type option, Type parameter, IReadOnlyList<Type> ownerArguments)
    {
        var owner = parameter.DeclaringType;
        Type Resolve(Type type)
        {
            return type != parameter && type.IsGenericParameter && type.DeclaringMethod is null && type.DeclaringType == owner
                ? ownerArguments[type.GenericParameterPosition]
                : type;
        }

        var parameters = option.GetGenericArguments();
        List<Type[]> matches = [parameters];
        foreach (var constraint in parameter.GetGenericParameterConstraints())
            matches = [.. matches.SelectMany(match => Contracts(option)
                .Select(contract => Match(parameters, contract, constraint, match, Resolve))).OfType<Type[]>()];
        return Distinct(matches);
    }

    private static List<Type[]> Distinct(IEnumerable<Type[]> matches)
    {
        var distinct = new List<Type[]>();
        foreach (var match in matches.Where(match => !distinct.Any(known => known.SequenceEqual(match))))
            distinct.Add(match);
        return distinct;
    }

    private static IEnumerable<Type> Targets(Type slot)
    {
        if (!slot.IsGenericParameter)
            return [slot];
        return slot.GetGenericParameterConstraints().SelectMany(Targets);
    }

    private static IEnumerable<Type> Contracts(Type type)
    {
        for (var current = type; current is not null; current = current.BaseType)
            yield return current;
        foreach (var contract in type.GetInterfaces())
            yield return contract;
    }

    // Returns the refined arguments, or null when the pattern cannot match. Resolve maps a parameter of the actual side to what is known about it.
    private static Type[]? Match(Type[] parameters, Type pattern, Type actual, Type[] known, Func<Type, Type>? resolve = null)
    {
        var arguments = (Type[])known.Clone();
        return Unify(pattern, actual) ? arguments : null;

        bool Unify(Type pattern, Type actual)
        {
            if (resolve is not null)
                actual = resolve(actual);
            if (pattern == actual)
                return true;
            var index = pattern.IsGenericParameter ? Array.IndexOf(parameters, pattern) : -1;
            if (index >= 0)
            {
                var merged = Merge(arguments[index], actual);
                if (merged is null)
                    return false;
                arguments[index] = merged;
                return true;
            }
            if (pattern.IsGenericParameter || actual.IsGenericParameter)
                return true;
            if (!pattern.IsGenericType || !actual.IsGenericType || pattern.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
                return false;
            foreach (var (child, argument) in pattern.GetGenericArguments().Zip(actual.GetGenericArguments()))
            {
                if (!Unify(child, argument))
                    return false;
            }
            return true;
        }
    }

    // Combines what two partial bindings of one argument know. A generic parameter on either side is unknown.
    private static Type? Merge(Type known, Type actual)
    {
        if (known == actual || actual.IsGenericParameter)
            return known;
        if (known.IsGenericParameter)
            return actual;
        if (!known.IsGenericType || !actual.IsGenericType || known.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
            return null;
        var pairs = known.GetGenericArguments().Zip(actual.GetGenericArguments()).ToArray();
        var arguments = new Type[pairs.Length];
        for (var i = 0; i < pairs.Length; i++)
        {
            var merged = Merge(pairs[i].First, pairs[i].Second);
            if (merged is null)
                return null;
            arguments[i] = merged;
        }
        try
        {
            return known.GetGenericTypeDefinition().MakeGenericType(arguments);
        }
        catch (ArgumentException) when (arguments.Any(argument => argument.ContainsGenericParameters))
        {
            // An open argument may not show that it satisfies a constraint yet. Keep what was known.
            return known;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
