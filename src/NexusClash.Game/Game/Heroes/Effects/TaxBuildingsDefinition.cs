using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: every finished building of the Side adds Goods to its Stockpile.</summary>
[GlobalClass]
public sealed partial class TaxBuildingsDefinition : AbilityEffectDefinition
{
    /// <summary>How much each building adds.</summary>
    [Export] public int Amount { get; set; }
    /// <summary>The ids of the Goods it may be; each building adds the one the Side has least of.</summary>
    [Export] public string[] Goods { get; set; } = [];

    public override AbilityEffect ToRecord() => new TaxBuildings(Amount, AuthoredIds.ToIds(Goods));
}
