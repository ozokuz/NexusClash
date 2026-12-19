using NexusClash.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>
/// Auto-rearm: with it on, a Combat robot whose Magazine runs empty goes to Rearm at the nearest
/// friendly Munitions Factory and then carries on with its Orders; with it off (the default) it stops
/// and waits, dropping its Order queue.
/// </summary>
public sealed partial class CombatRobotLogic
{
    private bool _autoRearm;

    /// <summary>True when this robot goes to Rearm by itself once its Magazine runs empty.</summary>
    public bool AutoRearm => _autoRearm;

    /// <summary>Sets Auto-rearm; only the Auto-rearm Order (and a LAN Guest's snapshot) should call this.</summary>
    internal void SetAutoRearm(bool enabled) => _autoRearm = enabled;

    /// <summary>
    /// The Magazine just ran empty during an Order or idle auto-fire. With Auto-rearm on the robot goes to
    /// Rearm, keeping <paramref name="targetToResume"/> or (when <paramref name="resumeAttackMove"/>) its
    /// Attack-move as the next thing to do; with it off, or with no Munitions Factory, it stops.
    /// </summary>
    private void HandleEmptyMagazine(
        Robot owner, MoveToTarget? activeMover, SideEntity? targetToResume, bool resumeAttackMove, MatchController? controller)
    {
        if (!_autoRearm)
        {
            owner.OrderQueue.Clear();
            StopAndWaitForNewOrder(activeMover, MagazineEmptyNote);
            return;
        }

        if (resumeAttackMove)
        {
            owner.OrderQueue.Prepend(new QueuedOrder(MatchOrderKind.AttackMove, _attackMovePoint, null, _attackMoveStoppingDistance));
        }

        if (!BeginRearming(owner, activeMover, targetToResume, controller))
        {
            owner.OrderQueue.Clear();
        }
    }
}
