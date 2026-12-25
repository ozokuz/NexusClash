namespace NexusClash.Entities.Units;

/// <summary>Operational state machine phases for a Combat unit's attack, move, and rearm orders.</summary>
public enum CombatUnitState
{
    Idle = 0,
    Moving = 1,
    Attacking = 2,
    Rearming = 3,
    WaitingForAmmo = 4,
    AttackMoving = 5,
    Charging = 6,
}
