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
using GoodSwaps = Godot.Collections.Dictionary<string, string>;

namespace NexusClash.Tests.Data;

/// <summary>
/// A field added to a definition Resource and its record does nothing until ToRecord() copies it. This fills every
/// exported field of every definition Resource with an unusual value; no field of its record may keep its default.
/// </summary>
[TestSuite]
public sealed class EveryFieldReachesItsRecordTests
{
    /// <summary>What no Resource authors, as <see cref="MatchDefinitions.PlayedIn"/> and <see cref="EnvironmentRecord.PlayedIn"/> work it out from the Match mode, or as a Host picks it (<see cref="MapEventSettings.Apply"/>, <see cref="WorldModifiers"/>).</summary>
    private const string SetByTheMode = "BuildingRecord.Credits, EnvironmentRecord.Air, EnvironmentRecord.ComingDeposits, EnvironmentRecord.CostSwaps, EnvironmentRecord.Grounds, EnvironmentRecord.MovingFill, EnvironmentRecord.OpeningShelves, EnvironmentRecord.Patience, EnvironmentRecord.Prices, EnvironmentRecord.Recipes, EnvironmentRecord.TimedGround, EnvironmentRecord.Warmth, EnvironmentRecord.Weather, FactionRecord.Breathes, GoodRecord.PaperOn, MapEventsRecord.IsCallOnly, RawResourceRules.IsDoubled, RawResourceRules.IsOneVein, UnitRecord.Pack, WeaponRecord.Stick";

    [TestCase]
    [RequireGodotRuntime]
    public void NoFieldOfARecordKeepsItsDefault()
    {
        Type[] definitions = [.. typeof(UnitDefinition).Assembly.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(Resource)) && type.GetMethod("ToRecord") != null)];
        SortedSet<string> missing = [];
        foreach (Type definition in definitions)
        {
            CollectDefaults(definition.GetMethod("ToRecord")!.Invoke(Filled(definition, []), null)!, [], missing);
        }

        AssertThat(definitions).Contains(typeof(UnitDefinition));
        AssertThat(string.Join(", ", missing)).OverrideFailureMessage($"ToRecord() never sets: {string.Join(", ", missing)}").IsEqual(SetByTheMode);
    }

    /// <summary>
    /// A <paramref name="definition"/> with every field set. One that can hold another of its own type gets one, and that one none:
    /// <paramref name="around"/> has the types it is inside of.
    /// </summary>
    private static Resource Filled(Type definition, Type[] around)
    {
        var resource = (Resource)Activator.CreateInstance(definition)!;
        foreach (PropertyInfo field in definition.GetProperties().Where(field => field.IsDefined(typeof(ExportAttribute))))
        {
            if (Unusual(field.PropertyType, field.GetValue(resource), [.. around, definition]) is { } value)
            {
                field.SetValue(resource, value);
            }
        }

        return resource;
    }

    /// <summary>A value of <paramref name="type"/> no field has by default; null for what only shows, such as an icon.</summary>
    private static object? Unusual(Type type, object? usual, Type[] around) => usual switch
    {
        bool value => !value,
        int => 7,
        float => 0.77f,
        double => 0.77,
        string => "unusual",
        Vector2I => new Vector2I(7, 7),
        Enum => Enum.GetValues(type).Cast<object>().Last(),
        GoodCounts => new GoodCounts { ["unusual"] = 7 },
        GoodSwaps => new GoodSwaps { ["unusual"] = "other" },
        Array => OneOf(type.GetElementType()!, around),
        _ when type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Godot.Collections.Array<>) => Activator.CreateInstance(type, OneOf(type.GetGenericArguments()[0], around)),
        _ when type.IsAssignableTo(typeof(Resource)) && DefinitionOf(type) is { } definition && around.Count(outer => outer == definition) < 2 => Filled(definition, around),
        _ => null,
    };

    private static Array OneOf(Type element, Type[] around)
    {
        object? one = Unusual(element, element == typeof(string) ? string.Empty : element.IsValueType ? Activator.CreateInstance(element) : null, around);
        var array = Array.CreateInstance(element, one == null ? 0 : 1);
        if (one != null)
        {
            array.SetValue(one, 0);
        }

        return array;
    }

    /// <summary>The first type that can stand in a field of <paramref name="type"/>, which may be abstract; null when it has no record.</summary>
    private static Type? DefinitionOf(Type type) =>
        type.Assembly.GetTypes().FirstOrDefault(other => !other.IsAbstract && other.IsAssignableTo(type) && other.GetMethod("ToRecord") != null);

    /// <summary>Adds the fields <paramref name="record"/> leaves at their default; one inside another of its type is checked on the outer one.</summary>
    private static void CollectDefaults(object record, Type[] around, SortedSet<string> missing)
    {
        Type type = record.GetType();
        if (record is IEnumerable items)
        {
            foreach (object item in items)
            {
                CollectDefaults(item, around, missing);
            }

            return;
        }

        if (type.Assembly != typeof(UnitRecord).Assembly || type.IsEnum || record is DefinitionId || around.Contains(type))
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
                CollectDefaults(value, [.. around, type], missing);
            }
        }
    }
}
