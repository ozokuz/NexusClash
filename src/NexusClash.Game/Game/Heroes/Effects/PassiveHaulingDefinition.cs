using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero picks up Raw resources while Idle near a Deposit and drops them off in passing.</summary>
[GlobalClass]
public sealed partial class PassiveHaulingDefinition : AbilityEffectDefinition
{
    [Export] public float PickupRange { get; set; }
    [Export] public float DropRange { get; set; }
    [Export] public float SecondsPerGood { get; set; }
    [Export] public int Capacity { get; set; }
    /// <summary>True when it leaves alone the Deposits that give without end or that a rival uses.</summary>
    [Export] public bool IsFair { get; set; }

    public override AbilityEffect ToRecord() => new PassiveHauling(PickupRange, DropRange, SecondsPerGood, Capacity, IsFair);
}
