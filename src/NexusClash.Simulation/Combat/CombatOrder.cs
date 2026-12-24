namespace NexusClash.Simulation.Combat;

/// <summary>What a Combat unit is doing: the phases of its Attack, Move, Attack-move and Rearm Orders.</summary>
public enum CombatOrder
{
    Idle = 0,
    Moving = 1,
    Attacking = 2,
    Rearming = 3,
    WaitingForAmmo = 4,
    AttackMoving = 5,

    /// <summary>No Order of its player's: Idle, it went for an enemy past its weapon range, fights it, or walks back.</summary>
    Charging = 6,
}
