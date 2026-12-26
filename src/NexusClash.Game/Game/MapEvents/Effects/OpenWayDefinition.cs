using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Roads;

namespace NexusClash.MapEvents.Effects;

/// <summary>Makes a straight way through the whole Glade. <see cref="OpenWay"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OpenWayDefinition : EventEffectDefinition
{
    [Export] public RoadKind Road { get; set; } = RoadKind.Paved;

    /// <summary>How many cells the road goes on for on both sides.</summary>
    [Export] public int Beyond { get; set; }

    /// <summary>The building across it; empty for none.</summary>
    [Export] public string Gate { get; set; } = string.Empty;

    public override EventEffect ToRecord() => new OpenWay(Road, Beyond, Gate.Length > 0 ? new DefinitionId(Gate) : null);
}
