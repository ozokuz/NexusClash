using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a Deposit: the Hero is away for a while and brings some of its Raw resource back.</summary>
[GlobalClass]
public sealed partial class FetchFromDepositDefinition : AbilityEffectDefinition
{
    [Export] public int Amount { get; set; }
    [Export] public float AwaySeconds { get; set; }

    public override AbilityEffect ToRecord() => new FetchFromDeposit(Amount, AwaySeconds);
}
