namespace NexusClash.Simulation.Robots;

/// <summary>Where a Robot is in its Build Order. The numeric values travel over LAN.</summary>
public enum BuilderPhase
{
    Idle = 0,
    MovingToConstructionSite = 1,
    Building = 2,
}
