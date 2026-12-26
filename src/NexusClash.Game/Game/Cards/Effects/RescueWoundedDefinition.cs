using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Cards.Effects;

/// <summary>Units of the Side that fall lie wounded for a while, and Workers carry them to a bed.</summary>
[GlobalClass]
public sealed partial class RescueWoundedDefinition : CardEffectDefinition
{
    /// <summary>How long one lives where it lies.</summary>
    [Export] public int Seconds { get; set; }

    /// <summary>How fast a Worker walks with one, as a share of its pace.</summary>
    [Export] public float CarrySpeed { get; set; } = 1f;

    /// <summary>How far one goes for the next by itself, in metres.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>The id of the Good that makes one whole that eats, and how many it takes.</summary>
    [Export] public string Living { get; set; } = string.Empty;
    [Export] public int LivingAmount { get; set; } = 1;

    /// <summary>The same for one with a battery.</summary>
    [Export] public string Robots { get; set; } = string.Empty;
    [Export] public int RobotsAmount { get; set; } = 1;

    public override CardEffect ToRecord() =>
        new RescueWounded(Seconds, CarrySpeed, Reach, new GoodAmount(new DefinitionId(Living), LivingAmount), new GoodAmount(new DefinitionId(Robots), RobotsAmount));
}
