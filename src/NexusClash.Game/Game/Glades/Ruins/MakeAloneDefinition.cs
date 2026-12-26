using Godot;
using NexusClash.Simulation.Glades;

namespace NexusClash.Glades.Ruins;

/// <summary>Editor-authored <see cref="MakeAlone"/>, which has the rules in full.</summary>
[GlobalClass]
public sealed partial class MakeAloneDefinition : RuinDefinition
{
    public override RuinRecord ToRecord() => new MakeAlone();
}
