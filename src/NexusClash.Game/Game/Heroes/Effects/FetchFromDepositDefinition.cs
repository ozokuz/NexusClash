using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast on a Deposit: the Hero is away for a while and brings some of its Raw resource back.</summary>
[GlobalClass]
public sealed partial class FetchFromDepositDefinition : AbilityEffectDefinition
{
    [Export] public int Amount { get; set; }
    [Export] public float AwaySeconds { get; set; }

    /// <summary>How far from where it left it may land at the most, in metres.</summary>
    [Export] public float ReturnDistance { get; set; }

    /// <summary>Only from a Deposit no rival uses and that runs out, and for its Freight.</summary>
    [Export] public bool IsFair { get; set; }

    public override AbilityEffect ToRecord() => new FetchFromDeposit(Amount, AwaySeconds, ReturnDistance, IsFair);
}
