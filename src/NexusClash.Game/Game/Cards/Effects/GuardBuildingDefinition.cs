using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards.Effects;

/// <summary>The next Scheme of a rival on the building, or on one of its Team that touches it, fails and its sender is exposed.</summary>
[GlobalClass]
public sealed partial class GuardBuildingDefinition : CardEffectDefinition
{
    /// <summary>How near a rival needs a Unit or a building to see it, in metres.</summary>
    [Export] public float SeenWithin { get; set; }

    public override CardEffect ToRecord() => new GuardBuilding(SeenWithin);
}
