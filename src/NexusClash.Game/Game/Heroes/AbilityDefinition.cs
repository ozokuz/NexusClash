using System;
using Godot;
using NexusClash.Match;
using NexusClash.Data;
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

    /// <summary>What it does; the numbers of its <see cref="Effect"/> go in as <see cref="DataText"/> says (<see cref="Describe"/>).</summary>
    [Export] public string Description { get; set; } = string.Empty;
    [Export] public Texture2D? Icon { get; set; }
    [Export] public AbilityKind Kind { get; set; }
    /// <summary>What the player picks to cast it.</summary>
    [Export] public AbilityTargeting Targeting { get; set; }
    /// <summary>Which of the Units or buildings that takes are left out.</summary>
    [Export] public AbilityTargetLimits TargetLimits { get; set; }
    /// <summary>Seconds until it can be cast again; for an Active ability, after it is turned off.</summary>
    [Export] public float CooldownSeconds { get; set; }
    /// <summary>How far from the Hero its point or target may lie, in metres; 0 for any distance. Unused without one.</summary>
    [Export] public float CastRange { get; set; }
    /// <summary>What each choice the player has is worth to the effect, such as the share of a Good to spend; empty for an ability without one.</summary>
    [Export] public float[] Choices { get; set; } = [];
    /// <summary>What each of <see cref="Choices"/> is called on its button.</summary>
    [Export] public string[] ChoiceNames { get; set; } = [];
    [Export] public AbilityEffectDefinition? Effect { get; set; }
    /// <summary>What it leaves on the ground for a while, drawn by an <see cref="AbilityAreaVisual"/>; none for most.</summary>
    [Export] public PackedScene? AreaScene { get; set; }

    /// <summary>What it is in a Match mode without combat, for one that would mean nothing there; null when it stays the same.</summary>
    [Export] public AbilityDefinition? WithoutCombat { get; set; }

    /// <summary>The seconds it counts down from once used, a Passive one after it did something; 0 when it never does.</summary>
    public float FullCooldown => Kind == AbilityKind.Passive ? Effect?.RechargeSeconds ?? 0f : CooldownSeconds;

    /// <summary>The <see cref="Description"/> with its numbers, as they are at the <paramref name="pace"/> of the match.</summary>
    public string Describe(PaceDefinition? pace = null) => DataText.Fill(Description, this, pace == null ? null : pace.AsPlayed);

    /// <summary>What its choice <paramref name="number"/>, from 1, is called.</summary>
    public string ChoiceName(int number) => number <= ChoiceNames.Length ? ChoiceNames[number - 1] : number.ToString();

    public AbilityRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Kind = Kind,
        Targeting = Targeting,
        TargetLimits = TargetLimits,
        CooldownSeconds = CooldownSeconds,
        CastRange = CastRange,
        Choices = [.. Choices],
        Effect = Effect?.ToRecord() ?? throw new InvalidOperationException($"Ability '{Id}' has no Effect."),
        WithoutCombat = WithoutCombat?.ToRecord(),
    };
}
