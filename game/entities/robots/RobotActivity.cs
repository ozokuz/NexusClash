namespace NexusClash.Entities.Robots;

/// <summary>High-level activity state reported by a Robot for selection UI and healing eligibility.</summary>
public enum RobotActivity
{
    Idle = 0,
    Moving = 1,
    Gathering = 2,
    ReturningCargo = 3,
    Unloading = 4,
    Attacking = 5,
    Rearming = 6,
    WaitingForAmmo = 7,
    Building = 8
}
