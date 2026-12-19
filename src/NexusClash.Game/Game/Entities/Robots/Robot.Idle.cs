using NexusClash.Match;

namespace NexusClash.Entities.Robots;

public sealed partial class Robot
{
    /// <summary>
    /// True when this Robot is Idle: no Order, an empty Order queue, and not fighting, gathering, building,
    /// rearming or recovering health at an HQ. Whatever ended its last Order (it arrived, or its Station or
    /// Construction site is gone) does not matter. A full-health Robot standing at the HQ is Idle.
    /// </summary>
    public bool IsIdle(MatchController? match = null)
    {
        if (!IsAlive || OrderQueue.Count > 0)
        {
            return false;
        }

        if (!_isNetworkProxy && IsBound)
        {
            return _simulation!.IsRobotIdle(_id) && !(Combat != null && Combat.IsAutoFiring(match));
        }

        // A LAN Guest's Robots are proxies: only their replicated activity is known.
        if (_isNetworkProxy ? Activity != RobotActivity.Idle : HasCurrentOrder)
        {
            return false;
        }

        if (!_isNetworkProxy && Combat != null && Combat.IsAutoFiring(match))
        {
            return false;
        }

        return !IsRecoveringAtHq(match);
    }

    /// <summary>A damaged Robot within heal range of its Side's HQ is recovering health there, not Idle.</summary>
    private bool IsRecoveringAtHq(MatchController? match) => IsDamaged && IsWithinOwnHqHealRange(match);
}
