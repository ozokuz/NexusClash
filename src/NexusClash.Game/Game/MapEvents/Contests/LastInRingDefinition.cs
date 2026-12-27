using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>An arena for Heroes. <see cref="LastInRing"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LastInRingDefinition : FieldContestDefinition
{
    [Export] public float Radius { get; set; }

    /// <summary>For how long it is open at most.</summary>
    [Export] public int RingSeconds { get; set; }

    /// <summary>For how long it is open at least, so that a third one can still come.</summary>
    [Export] public int LeastSeconds { get; set; }
    [Export] public int WinRenown { get; set; }

    /// <summary>For everybody else who didn't leave, beaten or not.</summary>
    [Export] public int StayRenown { get; set; }

    /// <summary>For how long a beaten Hero uses no abilities.</summary>
    [Export] public int SilentSeconds { get; set; }

    /// <summary>For how long one may be out of the ring before it has left it, in seconds: somebody may push it.</summary>
    [Export] public int GraceSeconds { get; set; }

    /// <summary>How far outside one lands that is thrown out, in metres.</summary>
    [Export] public float ThrownBy { get; set; }

    public override ContestRules ToRecord() => new LastInRing(Radius, RingSeconds, LeastSeconds, WinRenown, StayRenown, SilentSeconds, GraceSeconds, ThrownBy);
}
