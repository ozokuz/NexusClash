using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Heroes.Effects;

/// <summary>Cast at a point: the Hero's body blows up and the Hero leaps there on foot, until it has the Goods to rebuild the body.</summary>
[GlobalClass]
public sealed partial class LeaveBodyDefinition : AbilityEffectDefinition
{
    /// <summary>The id of the Unit it is on foot.</summary>
    [Export] public string OnFoot { get; set; } = string.Empty;
    [Export, Paced(PacedBy.Damage)] public int Damage { get; set; }
    [Export] public float BlastRadius { get; set; }
    /// <summary>How fast it leaps, in metres per second; it goes over buildings and Cliffs.</summary>
    [Export] public float LeapSpeed { get; set; }
    /// <summary>The id of the Good that rebuilds the body.</summary>
    [Export] public string Good { get; set; } = string.Empty;
    [Export] public int RebuildGoods { get; set; }

    public override AbilityEffect ToRecord() => new LeaveBody(new DefinitionId(OnFoot), Damage, BlastRadius, new LeapToPoint(LeapSpeed, OverBuildings: true, OverCliffs: true), new DefinitionId(Good), RebuildGoods);
}
