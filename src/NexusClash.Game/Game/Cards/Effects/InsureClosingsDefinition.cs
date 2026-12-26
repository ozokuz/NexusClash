using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>Pays once when somebody else closes a building of the Side. <see cref="InsureClosings"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class InsureClosingsDefinition : CardEffectDefinition
{
    /// <summary>What the Side gets.</summary>
    [Export] public int Credits { get; set; }

    public override CardEffect ToRecord() => new InsureClosings(Credits);
}
