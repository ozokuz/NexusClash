using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Views;

/// <summary>What everyone who sees a building sees of the ways of working that research opened. A building without any of them has none.</summary>
public sealed partial record KnowHowView
{
    /// <summary>True when it shares one crew with another building: the same sign hangs at both.</summary>
    public bool IsTied { get; init; }

    /// <summary>Which building that is; none for a viewer of another Team who doesn't see that one too.</summary>
    public EntityId Partner { get; init; }

    /// <summary>True while that crew is over there.</summary>
    public bool RestsForPartner { get; init; }

    /// <summary>How long until a pit falls in that nothing holds up, or a furnace cracks that has no fuel; null while there is some, and for any other building.</summary>
    public int? SecondsToFallIn { get; init; }

    /// <summary>How fast the drive beside it makes it go, in percent; 0 while none drives it.</summary>
    public int DrivenPercent { get; init; }

    /// <summary>What turns a wheel; none for any other building.</summary>
    public DriveSpot Spot { get; init; }

    /// <summary>True for a wheel that is locked.</summary>
    public bool IsLocked { get; init; }

    /// <summary>True for a wheel that a Storm turns too fast.</summary>
    public bool RunsWild { get; init; }

    /// <summary>For how much longer everybody of its Side serves it alone (<see cref="Definitions.RushOrders"/>), in seconds; null for any other building.</summary>
    public int? RushSeconds { get; init; }

    /// <summary>True for one built after a pattern, or for a site where that is done from a kit.</summary>
    public bool IsCopy { get; init; }

    /// <summary>The badly damaged building of its type that stops them all, for its own Team; none for anybody else.</summary>
    public EntityId FaultAt { get; init; }

    /// <summary>For the Master's of its type, how much of the skill is there, in percent, which a rival isn't told (it reads 0 or 100); null for any other building.</summary>
    public int? MasterPercent { get; init; }

    /// <summary>True for one where a master is at work now.</summary>
    public bool HasMaster { get; init; }

    /// <summary>The pressure of a boiler; null for any other building.</summary>
    public PressureView? Pressure { get; init; }
}

/// <summary>The gauge of a boiler.</summary>
/// <param name="Percent">Where the needle stands.</param>
/// <param name="IsRed">True while that is in the red.</param>
/// <param name="WantsRed">True when its player wants it there. Another Team sees only what the needle does.</param>
/// <param name="HasCracked">True once it is about to blow up.</param>
public sealed record PressureView(int Percent, bool IsRed, bool WantsRed, bool HasCracked);
