using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial record MatchSettings
{
    private const string ModifiersKey = "world_modifiers";

    /// <summary>What the Host changes about the world. A world or a mode in which one of them does nothing leaves it alone.</summary>
    public ValueList<WorldModifier> Modifiers { get; init; } = [];

    /// <summary><see cref="Modifiers"/> as the match is played: only those that change something in its world and its mode.</summary>
    public ValueList<WorldModifier> PlayedModifiers => Modifiers.Count == 0 ? Modifiers : [.. Modifiers.Where(MatchConfig.OfferedModifiers(Environment, Mode).Contains)];

    /// <summary>These settings with <paramref name="modifier"/> at <paramref name="index"/>; null takes away the one there. One of the same kind elsewhere goes.</summary>
    public MatchSettings WithModifier(int index, WorldModifier? modifier)
    {
        List<WorldModifier> modifiers = [.. PlayedModifiers];
        if (index < modifiers.Count)
        {
            modifiers.RemoveAt(index);
        }

        if (modifier is WorldModifier chosen)
        {
            modifiers.RemoveAll(each => each.Kind == chosen.Kind);
            modifiers.Insert(Math.Min(index, modifiers.Count), chosen);
        }

        return this with { Modifiers = [.. modifiers] };
    }

    /// <summary>Each as its number, and the world a Storm is borrowed from after a colon.</summary>
    internal static void WriteModifiers(ConfigFile file, string section, ValueList<WorldModifier> modifiers) =>
        file.SetValue(section, ModifiersKey, modifiers.Select(modifier => modifier.StormOf is DefinitionId world ? $"{(int)modifier.Kind}:{world.Value}" : $"{(int)modifier.Kind}").ToArray());

    internal static ValueList<WorldModifier> ReadModifiers(ConfigFile file, string section)
    {
        if (file.GetValue(section, ModifiersKey, Array.Empty<string>()) is not { VariantType: Variant.Type.PackedStringArray } saved)
        {
            return [];
        }

        List<WorldModifier> modifiers = [];
        foreach (string text in saved.AsStringArray())
        {
            string[] parts = text.Split(':', 2);
            if (!int.TryParse(parts[0], out int kind))
            {
                return [];
            }

            modifiers.Add(new WorldModifier((WorldModifierKind)kind, parts.Length > 1 && parts[1].Length > 0 ? new DefinitionId(parts[1]) : null));
        }

        ValueList<WorldModifier> read = [.. modifiers];
        return WorldModifiers.AreSound(read) ? read : [];
    }
}
