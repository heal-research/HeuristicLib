using System.Reflection;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Matches CLR signatures structurally for description binding, catalog matches and document reading.</summary>
/// <remarks>
/// A match lists the configuration's arguments in declaration order. An unbound argument remains the configuration's own
/// generic parameter. Any other generic parameter, such as one that a partially bound slot leaves open, stands for an unknown
/// type: it fits anything and binds nothing, while the known parts around it still have to agree. A slot typed by a generic
/// parameter accepts what all of its type constraints accept. Inference unifies type arguments exactly. A closed configuration
/// has nothing to infer and fits by CLR assignability, which includes declared variance, as far as the slot is known.
/// </remarks>
internal static class GenericBinding
{
    /// <summary>Closes a definition for its arguments. The definition stays open while one of them is open.</summary>
    /// <returns>The reason in place of a type when the constraints reject the arguments.</returns>
    internal static (Type? Type, ArgumentException? Rejection) Close(Type definition, Type[] arguments)
    {
        if (!definition.ContainsGenericParameters || arguments.Any(argument => argument.ContainsGenericParameters))
            return (definition, null);
        try
        {
            return (definition.MakeGenericType(arguments), null);
        }
        catch (ArgumentException rejection)
        {
            return (null, rejection);
        }
    }

    /// <summary>Replaces the parameters of a configuration in the type of one of its members.</summary>
    /// <remarks>Open arguments may not show yet that they satisfy a constraint. The member type then stays as declared.</remarks>
    /// <exception cref="ArgumentException">Known arguments violate a constraint of the member type.</exception>
    internal static Type Substitute(Type member, Type configuration, IReadOnlyList<Type> arguments)
    {
        if (!member.ContainsGenericParameters)
            return member;
        if (member.IsGenericParameter)
            return member.DeclaringType == configuration ? arguments[member.GenericParameterPosition] : member;
        if (member.IsArray)
        {
            var element = Substitute(member.GetElementType()!, configuration, arguments);
            return member.IsSZArray ? element.MakeArrayType() : element.MakeArrayType(member.GetArrayRank());
        }
        if (!member.IsGenericType)
            return member;
        var parts = member.GetGenericArguments().Select(part => Substitute(part, configuration, arguments)).ToArray();
        try
        {
            return member.GetGenericTypeDefinition().MakeGenericType(parts);
        }
        catch (ArgumentException) when (parts.Any(part => part.ContainsGenericParameters))
        {
            return member;
        }
    }

    /// <summary>The generic parameters that a type mentions, at any depth.</summary>
    internal static IEnumerable<Type> MentionedParameters(Type type)
    {
        if (type.IsGenericParameter)
            return [type];
        IEnumerable<Type> parts = type.HasElementType ? [type.GetElementType()!] : type.GetGenericArguments();
        return parts.SelectMany(MentionedParameters);
    }

    /// <summary>One match per contract of the configuration that fits the slot, starting from the arguments already known.</summary>
    /// <remarks>Several matches can agree on every argument. They still differ in how they would bind the slot's open parts.</remarks>
    internal static List<Type[]> Matches(Type configuration, Type slot, IReadOnlyList<Type>? known = null)
    {
        var parameters = configuration.GetGenericArguments();
        List<Type[]> matches = [known?.ToArray() ?? parameters];
        if (!configuration.ContainsGenericParameters && !slot.ContainsGenericParameters)
            return slot.IsAssignableFrom(configuration) ? matches : [];
        var varies = !configuration.ContainsGenericParameters;
        foreach (var target in Targets(slot))
            matches = [.. matches.SelectMany(match => Contracts(configuration)
                .Select(contract => Match(parameters, contract, target, match, varies: varies))).OfType<Type[]>()];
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

    // Returns the refined arguments, or null when the pattern cannot match. Resolve maps a parameter of the actual side to what
    // is known about it. A closed pattern can also match by the declared variance of its contracts.
    private static Type[]? Match(Type[] parameters, Type pattern, Type actual, Type[] known, Func<Type, Type>? resolve = null, bool varies = false)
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
            if (AreArraysOfOneKind(pattern, actual))
                return Unify(pattern.GetElementType()!, actual.GetElementType()!);
            if (!pattern.IsGenericType || !actual.IsGenericType || pattern.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
                return false;
            var declared = pattern.GetGenericTypeDefinition().GetGenericArguments();
            foreach (var (parameter, child, argument) in declared.Zip(pattern.GetGenericArguments(), actual.GetGenericArguments()))
            {
                if (!Unify(child, argument) && !(varies && Varies(parameter, child, argument)))
                    return false;
            }
            return true;
        }

        bool Varies(Type parameter, Type child, Type argument)
        {
            return (parameter.GenericParameterAttributes & GenericParameterAttributes.VarianceMask) switch
            {
                GenericParameterAttributes.Covariant => Converts(child, argument),
                GenericParameterAttributes.Contravariant => Converts(argument, child),
                _ => false
            };
        }

        // Whether a reference conversion exists as far as the types are known.
        bool Converts(Type from, Type to)
        {
            if (from.IsValueType || to.IsValueType)
                return false;
            return to == typeof(object) || Contracts(from).Any(contract => Unify(contract, to))
                || (AreArraysOfOneKind(from, to) && Converts(from.GetElementType()!, to.GetElementType()!));
        }
    }

    private static bool AreArraysOfOneKind(Type first, Type second)
    {
        return first.IsArray && second.IsArray && first.IsSZArray == second.IsSZArray && first.GetArrayRank() == second.GetArrayRank();
    }

    // Combines what two partial bindings of one argument know. A generic parameter on either side is unknown.
    private static Type? Merge(Type known, Type actual)
    {
        if (known == actual || actual.IsGenericParameter)
            return known;
        if (known.IsGenericParameter)
            return actual;
        if (AreArraysOfOneKind(known, actual))
        {
            var element = Merge(known.GetElementType()!, actual.GetElementType()!);
            return known.IsSZArray ? element?.MakeArrayType() : element?.MakeArrayType(known.GetArrayRank());
        }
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
