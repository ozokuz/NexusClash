using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side may build or make something that nobody may without it.</summary>
[GlobalClass]
public sealed partial class OpenContentDefinition : CardEffectDefinition
{
    /// <summary>The ids of the buildings, Units, recipes, kinds of road ("road_paved") and improvements ("bigger", "cleaner") it opens.</summary>
    [Export] public string[] Content { get; set; } = [];

    public override CardEffect ToRecord() => new OpenContent(AuthoredIds.ToIds(Content));
}
