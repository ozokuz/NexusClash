using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Units;

/// <summary>Editor-authored battery of a Unit, in a Match mode that has them: how long it lasts from full to flat.</summary>
[GlobalClass]
public sealed partial class BatteryDefinition : Resource
{
    /// <summary>Seconds of work, walking and fighting included.</summary>
    [Export] public int WorkSeconds { get; set; }

    /// <summary>Seconds of standing about.</summary>
    [Export] public int IdleSeconds { get; set; }

    public BatteryRecord ToRecord() => new() { WorkSeconds = WorkSeconds, IdleSeconds = IdleSeconds };
}
