using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: Retraining costs less in the Side's buildings near the Hero.</summary>
[GlobalClass]
public sealed partial class CheaperRetrainingDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    /// <summary>The share of each Good it saves, 0.2 for 20%.</summary>
    [Export] public float Discount { get; set; }

    public override AbilityEffect ToRecord() => new CheaperRetraining(Radius, Discount);
}
