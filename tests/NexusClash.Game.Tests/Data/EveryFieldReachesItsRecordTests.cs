using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GdUnit4;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using static GdUnit4.Assertions;
using GoodCounts = Godot.Collections.Dictionary<string, int>;

namespace NexusClash.Tests.Data;

/// <summary>
/// A field added to a definition Resource and its record does nothing until ToRecord() copies it. This fills every
/// exported field of every definition Resource with an unusual value; no field of its record may keep its default.
/// </summary>
[TestSuite]
public sealed class EveryFieldReachesItsRecordTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void NoFieldOfARecordKeepsItsDefault()
    {
        Type[] definitions = [.. typeof(UnitDefinition).Assembly.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(Resource)) && type.GetMethod("ToRecord") != null)];
        SortedSet<string> missing = [];
        foreach (Type definition in definitions)
        {
            CollectDefaults(definition.GetMethod("ToRecord")!.Invoke(Filled(definition), null)!, missing);
        }

        AssertThat(definitions).Contains(typeof(UnitDefinition));
        AssertThat(string.Join(", ", missing)).OverrideFailureMessage($"ToRecord() never sets: {string.Join(", ", missing)}").IsEmpty();
    }

    private static Resource Filled(Type definition)
    {
        var resource = (Resource)Activator.CreateInstance(definition)!;
        foreach (PropertyInfo field in definition.GetProperties().Where(field => field.IsDefined(typeof(ExportAttribute))))
        {
            if (Unusual(field.PropertyType, field.GetValue(resource)) is { } value)
            {
                field.SetValue(resource, value);
            }
        }

        return resource;
    }

    /// <summary>A value of <paramref name="type"/> no field has by default; null for what only shows, such as an icon.</summary>
    private static object? Unusual(Type type, object? usual) => usual switch
    {
        bool value => !value,
        int => 7,
        float => 0.77f,
        double => 0.77,
        string => "unusual",
        Vector2I => new Vector2I(7, 7),
        Enum => Enum.GetValues(type).Cast<object>().Last(),
        GoodCounts => new GoodCounts { ["unusual"] = 7 },
        Array => OneOf(type.GetElementType()!),
        _ when type.IsAssignableTo(typeof(Resource)) && DefinitionOf(type) is { } definition => Filled(definition),
        _ => null,
    };

    private static Array OneOf(Type element)
    {
        var array = Array.CreateInstance(element, 1);
        array.SetValue(Unusual(element, element == typeof(string) ? string.Empty : element.IsValueType ? Activator.CreateInstance(element) : null), 0);
        return array;
    }

    /// <summary>The first type that can stand in a field of <paramref name="type"/>, which may be abstract; null when it has no record.</summary>
    private static Type? DefinitionOf(Type type) =>
        type.Assembly.GetTypes().FirstOrDefault(other => !other.IsAbstract && other.IsAssignableTo(type) && other.GetMethod("ToRecord") != null);

    private static void CollectDefaults(object record, SortedSet<string> missing)
    {
        Type type = record.GetType();
        if (record is IEnumerable items)
        {
            foreach (object item in items)
            {
                CollectDefaults(item, missing);
            }

            return;
        }

        if (type.Assembly != typeof(UnitRecord).Assembly || type.IsEnum || record is DefinitionId)
        {
            return;
        }

        // A record that takes its values in a constructor can't miss one.
        object? unset = type.IsValueType || type.GetConstructor(Type.EmptyTypes) == null ? null : Activator.CreateInstance(type);
        foreach (PropertyInfo field in type.GetProperties().Where(field => field.SetMethod != null))
        {
            object? value = field.GetValue(record);
            if (unset != null && Equals(value, field.GetValue(unset)))
            {
                missing.Add($"{type.Name}.{field.Name}");
            }
            else if (value != null)
            {
                CollectDefaults(value, missing);
            }
        }
    }
}
