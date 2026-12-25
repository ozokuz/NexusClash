using System;
using Godot;
using NexusClash.Heroes.Effects;
using NexusClash.Heroes.Visuals;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes;

/// <summary>Editor-authored ability of a Hero: its id, name, description, icon, how it is used, and its effect.</summary>
[GlobalClass]
public sealed partial class AbilityDefinition : Resource
{
    /// <summary>The ability's stable id in lowercase snake_case, unique among all Heroes' abilities.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public AbilityKind Kind { get; set; }
    /// <summary>What the player picks to cast it.</summary>
    [Export] public AbilityTargeting Targeting { get; set; }
    /// <summary>Seconds until it can be cast again; for an Active ability, after it is turned off.</summary>
    [Export] public float CooldownSeconds { get; set; }
    /// <summary>How far from the Hero its point or building may lie, in metres; unused without one.</summary>
    [Export] public float CastRange { get; set; }
    [Export] public AbilityEffectDefinition? Effect { get; set; }
    /// <summary>What it leaves on the ground for a while, drawn by an <see cref="AbilityAreaVisual"/>; none for most.</summary>
    [Export] public PackedScene? AreaScene { get; set; }

    public AbilityRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Kind = Kind,
        Targeting = Targeting,
        CooldownSeconds = CooldownSeconds,
        CastRange = CastRange,
        Effect = Effect?.ToRecord() ?? throw new InvalidOperationException($"Ability '{Id}' has no Effect."),
    };
}
