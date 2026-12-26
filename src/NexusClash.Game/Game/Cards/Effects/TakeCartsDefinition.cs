using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The Side's fighters can take Carts of enemies and drive them home.</summary>
[GlobalClass]
public sealed partial class TakeCartsDefinition : CardEffectDefinition
{
    /// <summary>How long they have to be at it without being hit.</summary>
    [Export] public float Seconds { get; set; }

    /// <summary>How fast a fighter pulls a Cart, in percent of what a Worker does.</summary>
    [Export] public int SpeedPercent { get; set; }

    /// <summary>How much one of them takes from a shelf at a time.</summary>
    [Export] public int ShelfArmful { get; set; }

    public override CardEffect ToRecord() => new TakeCarts(Seconds, SpeedPercent, ShelfArmful);
}
