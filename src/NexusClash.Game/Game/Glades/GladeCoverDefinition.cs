using System;
using Godot;
using NexusClash.Data;
using NexusClash.Glades.Openings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Glades;

/// <summary>Editor-authored Cover of Glades: what it is made of and how one opens it.</summary>
[GlobalClass]
public sealed partial class GladeCoverDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>The worlds it grows in, by id; empty for all.</summary>
    [Export] public string[] Environments { get; set; } = [];

    /// <summary>What it is like, for what goes together when a Glade is put together from parts.</summary>
    [Export] public string[] Tags { get; set; } = [];

    /// <summary>What it is worth, in points.</summary>
    [Export] public int Value { get; set; }

    /// <summary>The ways to open it, the plain one first.</summary>
    [Export] public GladeOpeningDefinition[] Openings { get; set; } = [];

    /// <summary>True when people walk over it, and Carts would break in.</summary>
    [Export] public bool CarriesPeople { get; set; }

    /// <summary>True when a Storm closes it again, but for lanes that were opened to stay.</summary>
    [Export] public bool ClosesInStorm { get; set; }

    /// <summary>True when there is a gate in it, which looks like <see cref="Gate"/>.</summary>
    [Export] public bool HasGate { get; set; }

    /// <summary>Three cells wide, with its front along +Z.</summary>
    [Export] public PackedScene? Gate { get; set; }

    /// <summary>A scene with one cell of it in each child "A", "B" and "C", and in "Rest" what stays of a cell that was cut, if anything does. A few cells look like its child "Spire", if it has one.</summary>
    [Export] public PackedScene? Look { get; set; }

    /// <summary>Its colour on the Minimap.</summary>
    [Export] public Color MapColor { get; set; } = Colors.DarkGreen;

    public GladeCoverRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Environments = AuthoredIds.ToIds(Environments),
        CarriesPeople = CarriesPeople,
        HasGate = HasGate,
        ClosesInStorm = ClosesInStorm,
        Tags = AuthoredIds.ToIds(Tags),
        Value = Value,
        Openings = [.. Array.ConvertAll(Openings, opening => opening.ToRecord())],
    };
}
