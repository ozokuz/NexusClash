using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero gets HP back when a friendly Unit of some kinds is destroyed nearby.</summary>
[GlobalClass]
public sealed partial class SalvageAuraDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    [Export, Paced(PacedBy.Healing)] public int Hp { get; set; }
    /// <summary>The ids of the Units it works on.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new SalvageAura(Radius, Hp, AuthoredIds.ToIds(Units));
}
