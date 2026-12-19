using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Simulation.Robots;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    private readonly RobotOrderQueue _unboundOrderQueue = new();

    /// <summary>The Orders this Robot carries out one after another once its current Order is done: the match's queue for it.</summary>
    public RobotOrderQueue OrderQueue => SimulationState?.Queue ?? _unboundOrderQueue;

    /// <summary>
    /// True while the Robot is still carrying out an Order: moving, or its Worker or Combat robot
    /// behaviour is busy. A Combat robot firing at whatever comes in range while it stands is not.
    /// </summary>
    public bool HasCurrentOrder => SimulationState is RobotState state
        ? _simulation!.HasCurrentOrder(state)
        : (Mover != null && Mover.IsMoving)
            || (Worker != null && Worker.State != WorkerState.Idle)
            || (Combat != null && Combat.State != CombatRobotState.Idle);

    /// <summary>
    /// True when the last Order this Robot will carry out never ends by itself (Assign to Station),
    /// so nothing can be queued after it.
    /// </summary>
    public bool EndsWithLoopingOrder => IsBound && _simulation!.EndsWithLoopingOrder(_id);
}
