using NexusClash.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>The Combat robot's order state as the match state hash sees it.</summary>
public sealed partial class CombatRobotLogic
{
    /// <summary>Adds the Combat robot's order, targets, magazine and cooldowns to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add((int)_state);
        hasher.Add(_magazineCapacity);
        hasher.Add(_currentAmmo);
        hasher.Add(_shotCooldown);
        hasher.Add(_repathCooldown);
        hasher.Add(_explicitTarget);
        hasher.Add(_resumeAttackTarget);
        hasher.Add(_rearmFactory);
        hasher.Add(_attackMovePoint);
        hasher.Add(_attackMoveStoppingDistance);
        hasher.Add(_attackMoveHalted);
        hasher.Add(_autoRearm);
    }
}
