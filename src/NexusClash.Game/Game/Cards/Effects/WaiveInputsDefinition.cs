using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Buildings of the Side that make a Good need none of some others for it.</summary>
[GlobalClass]
public sealed partial class WaiveInputsDefinition : CardEffectDefinition
{
    /// <summary>The id of the Good that is made.</summary>
    [Export] public string Making { get; set; } = string.Empty;

    /// <summary>The ids of the Goods that aren't needed. One that no recipe of a match uses does no harm.</summary>
    [Export] public string[] Goods { get; set; } = [];

    public override CardEffect ToRecord() => new WaiveInputs(new DefinitionId(Making), [.. Array.ConvertAll(Goods, good => new DefinitionId(good))]);
}
