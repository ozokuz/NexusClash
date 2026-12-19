namespace NexusClash.Entities.Robots.Worker;

/// <summary>Operational state machine phases for a Worker's gather, build, and melee orders.</summary>
public enum WorkerState
{
    Idle = 0,
    MovingToDeposit = 1,
    Gathering = 2,
    MovingToStation = 3,
    Unloading = 4,
    Attacking = 5,
    MovingToConstructionSite = 6,
    Building = 7
}
