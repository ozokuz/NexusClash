namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>Operational state machine phases for a Combat robot's attack, move, and rearm orders.</summary>
public enum CombatRobotState
{
    Idle = 0,
    Moving = 1,
    Attacking = 2,
    Rearming = 3,
    WaitingForAmmo = 4,
    AttackMoving = 5
}
