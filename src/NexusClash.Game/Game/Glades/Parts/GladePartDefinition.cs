using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Parts;

/// <summary>Editor-authored part of a Glade that is put together (<see cref="GladePartsDefinition"/>): what players read of it, and what it goes with.</summary>
public abstract partial class GladePartDefinition : Resource
{
    /// <summary>The stable id in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it changes, with its numbers as <see cref="DataText"/> says; for whoever knows what is inside.</summary>
    [Export] public string Description { get; set; } = string.Empty;

    /// <summary>What it is like. Tags that clash are never together.</summary>
    [Export] public string[] Tags { get; set; } = [];

    /// <summary>What it is worth, in points; below 0 for what makes a Glade worse.</summary>
    [Export] public int Value { get; set; }

    /// <summary>How likely it is beside the others of its kind; 0 for never.</summary>
    [Export] public int Weight { get; set; } = 1;

    /// <summary>The ids of the Environments it is in; empty for all.</summary>
    [Export] public string[] Environments { get; set; } = [];

    /// <summary>All it does.</summary>
    public abstract IEnumerable<EventEffectDefinition> Effects { get; }

    /// <summary>The <see cref="Description"/> with its numbers.</summary>
    public string Describe() => DataText.Fill(Description, this);

    protected static ValueList<EventEffect> ToEffects(EventEffectDefinition[] effects) => [.. Array.ConvertAll(effects, effect => effect.ToRecord())];
}
