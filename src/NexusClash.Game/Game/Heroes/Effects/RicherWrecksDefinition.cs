using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Passive: the Side's own buildings that are destroyed near the Hero leave more of a Good.</summary>
[GlobalClass]
public sealed partial class RicherWrecksDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Good.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public float Radius { get; set; }
    /// <summary>How many times as much they leave.</summary>
    [Export] public float Factor { get; set; }

    public override AbilityEffect ToRecord() => new RicherWrecks(new DefinitionId(Good), Radius, Factor);
}
