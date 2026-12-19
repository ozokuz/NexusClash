using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    /// <summary>How many Orders wait in this Robot's queue, as the match view shows it; 0 to another Team.</summary>
    public int QueuedOrderCount => ShownDetail?.QueuedOrders ?? 0;

    /// <summary>
    /// True when the last Order this Robot will carry out never ends by itself (Assign to Station),
    /// so nothing can be queued after it.
    /// </summary>
    public bool EndsWithLoopingOrder => ShownDetail?.EndsWithLoopingOrder ?? false;
}
