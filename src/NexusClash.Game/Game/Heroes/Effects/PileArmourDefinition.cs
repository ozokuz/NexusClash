using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Hero takes Piles of a Good near it as armour, and sends what is too much to the Stockpile.</summary>
[GlobalClass]
public sealed partial class PileArmourDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public float Radius { get; set; }
    [Export] public int ArmourPerGood { get; set; }
    [Export] public int MaxArmour { get; set; }

    public override AbilityEffect ToRecord() => new PileArmour(new DefinitionId(Good), Radius, ArmourPerGood, MaxArmour);
}
