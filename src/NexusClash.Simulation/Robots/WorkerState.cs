namespace NexusClash.Simulation.Robots;

/// <summary>Where a Worker is in its gather, build or melee Order. The numeric values travel over LAN.</summary>
public enum WorkerState
{
    Idle = 0,
    MovingToDeposit = 1,
    Gathering = 2,
    MovingToStation = 3,
    Unloading = 4,
    Attacking = 5,
    MovingToConstructionSite = 6,
    Building = 7,
}
