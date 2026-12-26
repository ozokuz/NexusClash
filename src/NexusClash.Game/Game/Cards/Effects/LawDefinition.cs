using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Editor-authored law that can be voted on; <see cref="LawRecord"/> has the rules.</summary>
[GlobalClass]
public sealed partial class LawDefinition : Resource
{
    [Export] public string Id { get; set; } = string.Empty;

    /// <summary>What it is called, with {Side} for the Side it is against.</summary>
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>What it does for everybody, or what nobody should do.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>What it lays on every Side.</summary>
    [Export] public CardEffectDefinition[] Effects { get; set; } = [];

    /// <summary>On for one against a Side that whoever calls the vote names.</summary>
    [Export] public bool NamesSide { get; set; }

    public LawRecord ToRecord() => new(new DefinitionId(Id), [.. Array.ConvertAll(Effects, effect => effect.ToRecord())], NamesSide);
}
