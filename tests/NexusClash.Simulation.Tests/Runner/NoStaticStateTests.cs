using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using NexusClash.Simulation.Matches;
using Xunit;

namespace NexusClash.Simulation.Tests.Runner;

/// <summary>
/// The library holds no static mutable state, so many matches run in parallel in one process: every
/// static field is a constant or read-only, and none holds a collection that could be changed.
/// </summary>
public sealed class NoStaticStateTests
{
    [Fact]
    public void TheSimulationHasNoStaticMutableFields()
    {
        List<string> offenders = new();
        foreach (Type type in typeof(Match).Assembly.GetTypes())
        {
            if (type.IsDefined(typeof(CompilerGeneratedAttribute)) || type.Name.StartsWith('<'))
            {
                continue;
            }

            foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.IsLiteral)
                {
                    continue;
                }

                if (!field.IsInitOnly)
                {
                    offenders.Add($"{type.FullName}.{field.Name} is not read-only");
                }
                else if (IsMutableCollection(field.FieldType))
                {
                    offenders.Add($"{type.FullName}.{field.Name} is a mutable {field.FieldType.Name}");
                }
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    private static bool IsMutableCollection(Type type)
    {
        if (type.IsArray)
        {
            return true;
        }

        string? ns = type.Namespace;
        if (ns is "System.Collections.Immutable" or "System.Collections.Frozen")
        {
            return false;
        }

        return typeof(IEnumerable).IsAssignableFrom(type) && type != typeof(string);
    }
}
