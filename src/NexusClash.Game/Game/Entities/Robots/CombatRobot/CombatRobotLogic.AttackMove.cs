using Godot;
using NexusClash.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// The Combat robot's side of an Attack-move: walk to the point, stop to fight the highest-priority
/// visible enemy in weapon range, then carry on to the point.
/// </summary>
public sealed partial class CombatRobotLogic
{
    public const string MagazineEmptyNote = "Magazine empty";

    private Vector3 attackMovePoint;
    private float attackMoveStoppingDistance;
    private bool attackMoveHalted;

    /// <summary>The point this robot's Attack-move heads for; meaningful while <see cref="State"/> is <see cref="CombatRobotState.AttackMoving"/>.</summary>
    public Vector3 AttackMovePoint => attackMovePoint;

    /// <summary>Starts an Attack-move to <paramref name="destination"/>; the mover is already walking there.</summary>
    public void BeginAttackMove(Vector3 destination, float stoppingDistance)
    {
        explicitTarget = null;
        resumeAttackTarget = null;
        rearmFactory = null;
        lastStatusNote = string.Empty;
        attackMovePoint = destination;
        attackMoveStoppingDistance = stoppingDistance;
        attackMoveHalted = false;
        state = CombatRobotState.AttackMoving;
    }

    private void TickAttackMoving(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        SideEntity? target = controller != null
            ? AttackMoveTargeting.FindPriorityTargetInRange(owner, controller, weaponRange)
            : null;
        if (target != null)
        {
            EngageOnAttackMove(owner, activeMover, target, controller);
            return;
        }

        if (attackMoveHalted)
        {
            attackMoveHalted = false;
            if (activeMover != null
                && activeMover.TryValidateDestination(attackMovePoint, out Vector3 sampled, out Vector3[]? path)
                && activeMover.TryMoveToValidated(sampled, path, attackMoveStoppingDistance))
            {
                return;
            }

            activeMover?.Stop();
            state = CombatRobotState.Idle;
            return;
        }

        if (activeMover == null || !activeMover.IsMoving || activeMover.HasReachedDestination())
        {
            state = CombatRobotState.Idle;
        }
    }

    private void EngageOnAttackMove(Robot owner, MoveToTarget? activeMover, SideEntity target, MatchController? controller)
    {
        if (currentAmmo <= 0)
        {
            StopAttackMoveWithEmptyMagazine(owner, activeMover, controller);
            return;
        }

        if (activeMover != null && activeMover.IsMoving)
        {
            activeMover.Stop();
        }

        attackMoveHalted = true;
        CombatRobotTargeting.FaceTarget(owner, CombatRobotTargeting.GetEntityWorldPosition(target));
        if (shotCooldown > 0f)
        {
            return;
        }

        FireShot(owner, target, controller);
        if (currentAmmo <= 0)
        {
            StopAttackMoveWithEmptyMagazine(owner, activeMover, controller);
        }
    }

    /// <summary>
    /// The Magazine ran empty mid-Attack-move: with Auto-rearm on the robot Rearms and then carries on with
    /// the Attack-move; with it off it drops the Attack-move and waits for a new Order.
    /// </summary>
    private void StopAttackMoveWithEmptyMagazine(Robot owner, MoveToTarget? activeMover, MatchController? controller)
    {
        attackMoveHalted = false;
        HandleEmptyMagazine(owner, activeMover, null, resumeAttackMove: true, controller);
    }
}
