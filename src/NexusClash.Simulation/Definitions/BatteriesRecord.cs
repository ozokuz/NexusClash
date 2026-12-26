using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The rules of batteries in a Match mode that has them: which Units have one is Unit data (<see cref="UnitRecord.Battery"/>), and where they
/// charge is building data (<see cref="BuildingRecord.Charging"/>).
/// </summary>
public sealed record BatteriesRecord
{
    /// <summary>From how many thousandths of its battery a Unit leaves for a Charging Station by itself.</summary>
    public int LowPerMille { get; init; }

    /// <summary>From how many thousandths it does so even with a load in its hands or a Cart on the road, which it finishes until then.</summary>
    public int UrgentPerMille { get; init; }

    /// <summary>How many times faster a battery empties while its Unit moves a load.</summary>
    public int LoadFactor { get; init; } = 1;

    /// <summary>How many thousandths of its own battery a Unit gives another that asks for a little charge.</summary>
    public int GiftPerMille { get; init; }

    /// <summary>How long a Unit that found no way to charge waits until it looks again.</summary>
    public float LookSeconds { get; init; }

    /// <summary>How long it takes one person, or a Cart that wants to get by, to push a flat Unit out of the way.</summary>
    public float PushSeconds { get; init; }

    /// <summary>How fast two carry a flat Unit off, as a share of their own speed.</summary>
    public float CarrySpeed { get; init; }

    /// <summary>What a Side gets for a flat Unit of an enemy that it carried home.</summary>
    public GoodAmounts Prize { get; init; } = [];

    /// <summary>How much longer than the straight line a way counts as, when a player is shown how far a station reaches.</summary>
    public float DetourFactor { get; init; } = 1f;
}

/// <summary>A Unit's battery: how long it lasts from full to flat.</summary>
public sealed record BatteryRecord
{
    /// <summary>Seconds of work, walking and fighting included.</summary>
    public int WorkSeconds { get; init; }

    /// <summary>Seconds of standing about.</summary>
    public int IdleSeconds { get; init; }

    /// <summary>A full battery, in whole parts: a tick of standing uses <see cref="WorkSeconds"/> of them and a tick of work <see cref="IdleSeconds"/>, so nothing is rounded.</summary>
    public int Full => WorkSeconds * IdleSeconds * TickRate.TicksPerSecond;
}

/// <summary>What a building does for batteries, in a Match mode that has them.</summary>
public sealed record ChargingRecord
{
    /// <summary>How many Units charge there at once.</summary>
    public int Pads { get; init; }

    /// <summary>How long it takes from flat to full, with all the power the building wants.</summary>
    public float Seconds { get; init; }

    /// <summary>How far the pads lie apart, in a row through the middle of the building; 0 when Units charge standing at its wall.</summary>
    public float PadSpacing { get; init; }
}
