using NexusClash.Simulation.Power;

namespace NexusClash.Simulation.Views;

/// <summary>What anybody who looks at a building can tell of its power. Sent over LAN.</summary>
public enum PowerLook : byte
{
    /// <summary>Its lamps are off: nothing comes, or its circuit is off.</summary>
    Dark = 0,

    /// <summary>It gets less than it wants.</summary>
    Dim = 1,

    On = 2,
}

/// <summary>The power of a building as everyone sees it who sees the building: lamps, fire and how full its jars are.</summary>
/// <param name="IsLit">True while its fire burns, so that it smokes.</param>
/// <param name="ChargePercent">How full an Accumulator is; 0 for any other building.</param>
public sealed record BuildingPowerView(PowerLook Look, bool IsLit = false, int ChargePercent = 0)
{
    /// <summary>What only its Team knows; null for another Team's building.</summary>
    public BuildingPowerDetail? Detail { get; init; }
}

/// <summary>What a building does in its network. All power is in units; what is stored in units for one second.</summary>
/// <param name="Uses">What it uses while it has work; 0 for one that power does nothing for.</param>
/// <param name="Percent">How much of that it gets, or would get.</param>
/// <param name="NeedsPower">True when it stands still without any; else power stands in for part of its crew.</param>
/// <param name="Makes">What it makes while it runs.</param>
/// <param name="Island">What everything it hangs together with makes and uses; null when it hangs on no working Pylon.</param>
/// <param name="ColdStart">Its cold start; null while it needs none.</param>
public sealed record BuildingPowerDetail(
    PowerCircuit Circuit, int Uses, int Percent, bool NeedsPower, int Makes, int Stored, int Room, PowerTotalsView? Island, ColdStartView? ColdStart);

/// <summary>What a network, or all of those of a Side, makes, wants, uses and stores.</summary>
/// <param name="Wanted">What everything at work would use, had it all it wants.</param>
/// <param name="Stored">What the Accumulators hold, in units for one second.</param>
/// <param name="Room">What they could hold.</param>
public sealed record PowerTotalsView(int Made, int Wanted, int Used, int Stored, int Room)
{
    public bool IsShort => Used < Wanted;

    /// <summary>True for a Side that has its power switched off (<see cref="Orders.MatchOrderKind.SwitchPower"/>).</summary>
    public bool IsSwitchedOff { get; init; }
}

/// <summary>A Generator whose fire went out.</summary>
/// <param name="Workers">How many turn its wheel.</param>
/// <param name="Coming">How many more are on their way.</param>
/// <param name="SecondsLeft">How long enough of them still have to turn it.</param>
public sealed record ColdStartView(int Workers, int Coming, float SecondsLeft);
