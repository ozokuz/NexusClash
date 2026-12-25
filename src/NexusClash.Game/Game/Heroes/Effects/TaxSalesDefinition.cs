using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast: every rival pays a share of what it sold since the last settlement.</summary>
[GlobalClass]
public sealed partial class TaxSalesDefinition : AbilityEffectDefinition
{
    /// <summary>How much of it, in thousandths.</summary>
    [Export] public int PerMille { get; set; }

    public override AbilityEffect ToRecord() => new TaxSales(PerMille);
}
