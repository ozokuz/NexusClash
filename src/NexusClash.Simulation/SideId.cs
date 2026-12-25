namespace NexusClash.Simulation;

/// <summary>
/// Identifies one Side of a match by its Seat: Cyan holds Seat 1, Orange Seat 2, Lime Seat 3 and
/// Magenta Seat 4. The numeric values travel over LAN as one byte, so they must not change.
/// <see cref="Neutral"/> is the one owner that is no Side.
/// </summary>
public enum SideId
{
    Cyan = 0,
    Orange = 1,
    Lime = 2,
    Magenta = 3,

    /// <summary>
    /// The owner of what belongs to nobody. It has no Seat, Faction, Goods, Hero or HQ, gives no Orders and can't win or lose, so neither
    /// <see cref="SideIds.All"/> nor <see cref="MatchFormats.Sides"/> lists it: whatever goes over the Sides leaves it out.
    /// </summary>
    Neutral = 4,
}
