using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Changes numbers of match definitions by name, so the balance tool can try values without a build:
/// <c>units.boomer.Weapon.Damage=25</c>, <c>buildings.hovel.Cost.scrap=12</c>,
/// <c>buildings.fight_pit.Retrains.stabber.Seconds=10</c>, <c>factions.snaggletooths.BotPlan.SpareHousing=4</c>.
/// A step into a list is an item's id, what it makes or its number; into Goods it is the Good.
/// </summary>
internal static class DefinitionOverrides
{
    private const BindingFlags AnyCase = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;

    /// <summary>The properties an item of a list goes by, the first it has.</summary>
    private static readonly string[] _names = ["Id", "Factory", "To", "Building", "Unit", "Good"];

    public static MatchDefinitions With(MatchDefinitions from, IEnumerable<string> overrides)
    {
        object goods = from.Goods, units = from.Units, buildings = from.Buildings, recipes = from.Recipes, factions = from.Factions, modes = from.Modes, worlds = from.Environments, tuning = from.BotTuning;
        foreach (string line in overrides)
        {
            string[] halves = line.Split('=', 2, StringSplitOptions.TrimEntries);
            string[] path = halves[0].Split('.');
            if (halves.Length != 2 || path.Length < 2)
            {
                throw new ArgumentException($"\"{line}\" is not <kind>.<id>.<value>=<number>.");
            }

            try
            {
                Span<string> rest = path.AsSpan(1);
                switch (path[0].ToLowerInvariant())
                {
                    case "goods": goods = Changed(goods, rest, halves[1]); break;
                    case "units": units = Changed(units, rest, halves[1]); break;
                    case "buildings": buildings = Changed(buildings, rest, halves[1]); break;
                    case "recipes": recipes = Changed(recipes, rest, halves[1]); break;
                    case "factions": factions = Changed(factions, rest, halves[1]); break;
                    case "modes": modes = Changed(modes, rest, halves[1]); break;
                    case "environments": worlds = Changed(worlds, rest, halves[1]); break;
                    case "bot": tuning = Changed(tuning, rest, halves[1]); break;
                    default: throw new ArgumentException($"there is no \"{path[0]}\"");
                }
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new ArgumentException($"\"{line}\": {error.Message}.", error);
            }
        }

        return new MatchDefinitions(
            from.Rules, (BotTuningRecord)tuning, (ValueList<GoodRecord>)goods, (ValueList<UnitRecord>)units,
            (ValueList<BuildingRecord>)buildings, (ValueList<FactoryRecipeRecord>)recipes, (ValueList<FactionRecord>)factions, (ValueList<MatchModeRecord>)modes, (ValueList<EnvironmentRecord>)worlds);
    }

    /// <summary>A copy of <paramref name="from"/> with the value at the end of <paramref name="path"/> read from <paramref name="text"/>.</summary>
    private static object Changed(object from, ReadOnlySpan<string> path, string text)
    {
        if (from is GoodAmounts amounts)
        {
            DefinitionId good = new(path[0]);
            // The same Good adds up and keeps its place: a recipe's first output is what it is for.
            return GoodAmounts.Create([.. amounts, new GoodAmount(good, int.Parse(text, CultureInfo.InvariantCulture) - amounts[good])]);
        }

        if (from is IEnumerable list)
        {
            object?[] items = [.. list.Cast<object?>()];
            int index = IndexOf(items, path[0]);
            items[index] = path.Length == 1 ? Parsed(text, items[index]!.GetType()) : Changed(items[index]!, path[1..], text);
            return ListOf(from.GetType().GetGenericArguments()[0], items);
        }

        string name = path[0];
        PropertyInfo property = from.GetType().GetProperty(name, AnyCase) is { CanWrite: true } found
            ? found
            : throw new ArgumentException($"{from.GetType().Name} has no \"{name}\"");
        object? value = path.Length == 1
            ? Parsed(text, property.PropertyType)
            : Changed(property.GetValue(from) ?? throw new ArgumentException($"{property.Name} is empty"), path[1..], text);
        object copy = typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(from, null)!;
        property.SetValue(copy, value);
        return copy;
    }

    private static int IndexOf(object?[] items, string name)
    {
        int index = Array.FindIndex(items, item => NameOf(item) == name);
        if (index < 0 && (!int.TryParse(name, CultureInfo.InvariantCulture, out index) || index < 0 || index >= items.Length))
        {
            throw new ArgumentException($"there is no \"{name}\" among {string.Join(", ", items.Select(NameOf))}");
        }

        return index;
    }

    private static string? NameOf(object? item) =>
        item is DefinitionId ? item.ToString() : _names.Select(name => item?.GetType().GetProperty(name)?.GetValue(item)?.ToString()).FirstOrDefault(name => name != null);

    private static object? Parsed(string text, Type type)
    {
        Type target = Nullable.GetUnderlyingType(type) ?? type;
        if (text == "none" && (target != type || !type.IsValueType))
        {
            return null;
        }

        if (target.IsGenericType && target.GetGenericTypeDefinition() == typeof(ValueList<>))
        {
            Type item = target.GetGenericArguments()[0];
            return ListOf(item, [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(part => Parsed(part, item))]);
        }

        return target == typeof(DefinitionId) ? new DefinitionId(text)
            : target.IsPrimitive ? Convert.ChangeType(text, target, CultureInfo.InvariantCulture)
            : throw new ArgumentException($"a {target.Name} can't be set as a whole");
    }

    private static object ListOf(Type item, object?[] items) =>
        typeof(DefinitionOverrides).GetMethod(nameof(Listed), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(item).Invoke(null, [items])!;

    private static ValueList<T> Listed<T>(object?[] items) => ValueList.Create<T>([.. items.Cast<T>()]);
}
