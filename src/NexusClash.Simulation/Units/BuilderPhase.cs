namespace NexusClash.Simulation.Units;

/// <summary>Where a Unit is in its Build Order. The numeric values travel over LAN.</summary>
public enum BuilderPhase
{
    Idle = 0,
    MovingToConstructionSite = 1,
    Building = 2,
}
