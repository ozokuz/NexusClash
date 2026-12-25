namespace NexusClash.Entities.Buildings;

/// <summary>What a Production building is doing (the selection panel's status chip).</summary>
public enum FactoryStatus
{
    /// <summary>Nothing building and nothing waiting.</summary>
    Idle = 0,
    /// <summary>Building a unit, or about to start the next one.</summary>
    Producing = 1,
    /// <summary>The next queued unit is held up by missing goods or the Unit cap.</summary>
    Waiting = 2,
    /// <summary>Production paused by the player.</summary>
    Paused = 3
}
