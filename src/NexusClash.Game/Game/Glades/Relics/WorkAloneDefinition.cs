using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;

namespace NexusClash.Glades.Relics;

/// <summary>Editor-authored <see cref="WorkAlone"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class WorkAloneDefinition : RelicPowerDefinition
{
    public override RelicPower ToRecord() => new WorkAlone();
}
