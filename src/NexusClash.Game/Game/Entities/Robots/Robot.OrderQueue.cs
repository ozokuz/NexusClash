using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Systems.Orders;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    /// <summary>The Orders this Robot carries out one after another once its current Order is done.</summary>
    public RobotOrderQueue OrderQueue { get; } = new();

    /// <summary>
    /// True while the Robot is still carrying out an Order: moving, or its Worker or Combat robot
    /// behaviour is busy. A Combat robot firing at whatever comes in range while it stands is not.
    /// </summary>
    public bool HasCurrentOrder =>
        (Mover != null && Mover.IsMoving)
        || (Worker != null && Worker.State != WorkerState.Idle)
        || (Combat != null && Combat.State != CombatRobotState.Idle);

    /// <summary>
    /// True when the last Order this Robot will carry out never ends by itself (Assign to Station),
    /// so nothing can be queued after it.
    /// </summary>
    public bool EndsWithLoopingOrder
    {
        get
        {
            QueuedOrder? last = OrderQueue.Last;
            if (last != null)
            {
                return last.Value.IsLooping;
            }

            return Worker != null && Worker.IsOnLoopingOrder;
        }
    }

    /// <summary>Starts the next queued Order once the current one is done.</summary>
    private void TickOrderQueue(MatchController match)
    {
        if (OrderQueue.Count == 0 || HasCurrentOrder || !IsAlive)
        {
            return;
        }

        RobotCommandService.StartNextQueuedOrder(this, match);
    }
}
