namespace NexusClash.Simulation;

/// <summary>
/// Identifies one Side of a match by its Seat: Cyan holds Seat 1, Orange Seat 2, Lime Seat 3 and
/// Magenta Seat 4. The numeric values travel over LAN as one byte, so they must not change.
/// </summary>
public enum SideId
{
    Cyan = 0,
    Orange = 1,
    Lime = 2,
    Magenta = 3
}
