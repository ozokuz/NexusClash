using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast with a choice: spends a share of every Good for armour on Units nearby.</summary>
[GlobalClass]
public sealed partial class SpendForArmourDefinition : AbilityEffectDefinition
{
    [Export] public float Radius { get; set; }
    /// <summary>How much armour there is to share out for each 1 of Hoard spent.</summary>
    [Export] public float ArmourPerHoard { get; set; }
    /// <summary>The most armour one Unit gets.</summary>
    [Export] public int MaxArmour { get; set; }
    [Export] public float Seconds { get; set; }
    /// <summary>The ids of the Units it helps.</summary>
    [Export] public string[] Units { get; set; } = [];

    public override float Reach => Radius;

    public override AbilityEffect ToRecord() => new SpendForArmour(Radius, ArmourPerHoard, MaxArmour, Seconds, AuthoredIds.ToIds(Units));

    public override GoodAmounts CostOf(GoodAmounts stockpile, float choice) => SpendForArmour.CostOf(stockpile, choice);
}
