namespace NexusClash.Simulation.Units;

/// <summary>Where a Unit is in its gathering Order. The numeric values travel over LAN.</summary>
public enum GatheringPhase
{
    Idle = 0,
    MovingToDeposit = 1,
    Gathering = 2,
    MovingToStation = 3,
    Unloading = 4,

    /// <summary>On a Carry Order: on the way to where the Goods lie, or loading there.</summary>
    FetchingGoods = 5,

    /// <summary>On a Carry Order: on the way with the Goods, or unloading them.</summary>
    BringingGoods = 6,
}
