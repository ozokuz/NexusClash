using NexusClash.Match;

namespace NexusClash.Entities.Robots.CombatRobot;

/// <summary>The Combat robot's order state as the match state hash sees it.</summary>
public sealed partial class CombatRobotLogic
{
    /// <summary>Adds the Combat robot's order, targets, magazine and cooldowns to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add((int)state);
        hasher.Add(magazineCapacity);
        hasher.Add(currentAmmo);
        hasher.Add(shotCooldown);
        hasher.Add(repathCooldown);
        hasher.Add(explicitTarget);
        hasher.Add(resumeAttackTarget);
        hasher.Add(rearmFactory);
        hasher.Add(attackMovePoint);
        hasher.Add(attackMoveStoppingDistance);
        hasher.Add(attackMoveHalted);
        hasher.Add(autoRearm);
    }
}
