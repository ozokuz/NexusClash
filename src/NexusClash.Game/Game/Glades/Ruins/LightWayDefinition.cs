using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Ruins;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="LightWay"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class LightWayDefinition : RuinDefinition
{
    [Export] public int Cells { get; set; }

    /// <summary>How many times their pace people walk there.</summary>
    [Export] public float Pace { get; set; }

    /// <summary>How far beside the line from lamp to lamp somebody is still in their light, in metres.</summary>
    [Export] public float LightReach { get; set; }

    public override RuinRecord ToRecord() => new LightWay(Cells, Mathf.RoundToInt(Pace * 1000f), LightReach);
}
