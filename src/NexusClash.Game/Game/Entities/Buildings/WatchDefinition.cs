using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>Editor-authored view from a building that somebody keeps watch from.</summary>
[GlobalClass]
public sealed partial class WatchDefinition : Resource
{
    /// <summary>How far it sees with its crew in, in metres.</summary>
    [Export] public float SightRange { get; set; }

    /// <summary>How many levels of High ground above its own it sees onto.</summary>
    [Export] public int LevelsUp { get; set; }

    /// <summary>For how long it is quiet after it warned, in seconds.</summary>
    [Export] public float WarnSeconds { get; set; }

    /// <summary>On when it has a lamp its Side can light.</summary>
    [Export] public bool HasLamp { get; set; }

    public WatchRecord ToRecord() => new() { SightRange = SightRange, LevelsUp = LevelsUp, WarnSeconds = WarnSeconds, HasLamp = HasLamp };
}
