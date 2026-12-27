using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.MapEvents.Effects;

/// <summary>Held stakes become Claims, and the others are for sale. <see cref="StakesToClaims"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class StakesToClaimsDefinition : EventEffectDefinition
{
    /// <summary>What a Claim that can't be shared evenly is paid out at, in Credits.</summary>
    [Export] public int ClaimCredits { get; set; }

    /// <summary>What a Claim that nobody held costs, in Credits.</summary>
    [Export] public int SalePrice { get; set; }

    public override EventEffect ToRecord() => new StakesToClaims(ClaimCredits, SalePrice);
}
