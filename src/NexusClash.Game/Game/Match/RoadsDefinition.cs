using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;

namespace NexusClash.Match;

/// <summary>Editor-authored roads of a Match mode that has them.</summary>
[GlobalClass]
public sealed partial class RoadsDefinition : Resource
{
    [Export] public RoadKindDefinition? Dirt { get; set; }

    [Export] public RoadKindDefinition? Paved { get; set; }

    [Export] public RoadKindDefinition? RailBed { get; set; }

    /// <summary>What Carts leave on open ground; empty in a mode where they never leave the road.</summary>
    [Export] public RoadKindDefinition? Track { get; set; }

    /// <summary>How the build bar shows the tool that tears roads up.</summary>
    [Export] public RoadToolDefinition? TearUp { get; set; }

    /// <summary>What a crossing costs on top of the Rail-bed it lies in.</summary>
    [Export] public RoadPriceDefinition? Crossing { get; set; }

    /// <summary>How long one Worker takes to tear up a cell of any road.</summary>
    [Export] public float TearUpSeconds { get; set; }

    /// <summary>How far from its footprint a road still leads to a building, in metres.</summary>
    [Export] public float DoorReach { get; set; }

    /// <summary>How far from the last cell a Worker looks for the next one to work on, in metres.</summary>
    [Export] public float WorkReach { get; set; }

    /// <summary>How often new Rail-bed starts to stand in the way, in seconds. Each time changes the navmesh.</summary>
    [Export] public float RailBatchSeconds { get; set; }

    /// <summary>How close to the middle of a cell a Worker walks to work on it, in metres.</summary>
    [Export] public float StandReach { get; set; }

    /// <summary>How <paramref name="kind"/> is shown; null for no road.</summary>
    public RoadKindDefinition? Of(RoadKind kind) => kind switch
    {
        RoadKind.Dirt => Dirt,
        RoadKind.Paved => Paved,
        RoadKind.RailBed => RailBed,
        RoadKind.Track => Track,
        _ => null,
    };

    public RoadsRecord ToRecord() => new()
    {
        Dirt = Dirt?.ToRecord() ?? new RoadKindRecord(),
        Paved = Paved?.ToRecord() ?? new RoadKindRecord(),
        RailBed = RailBed?.ToRecord() ?? new RoadKindRecord(),
        Track = Track?.ToRecord(),
        Crossing = Crossing?.ToRecord() ?? new RoadPriceRecord(),
        TearUpSeconds = TearUpSeconds,
        DoorReach = DoorReach,
        WorkReach = WorkReach,
        RailBatchSeconds = RailBatchSeconds,
        StandReach = StandReach,
    };
}
