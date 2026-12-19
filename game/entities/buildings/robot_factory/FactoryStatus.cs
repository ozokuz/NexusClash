namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>What a Robot Factory is doing (the selection panel's status chip).</summary>
public enum FactoryStatus
{
    /// <summary>Nothing building and nothing waiting.</summary>
    Idle = 0,
    /// <summary>Building a robot, or about to start the next one.</summary>
    Producing = 1,
    /// <summary>The next queued robot is held up by missing goods or the Robot cap.</summary>
    Waiting = 2,
    /// <summary>Production paused by the player.</summary>
    Paused = 3
}
